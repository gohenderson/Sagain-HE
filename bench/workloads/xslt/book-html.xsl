<?xml version="1.0" encoding="UTF-8"?>
<!-- A DocBook-like book to HTML: template rules, modes, xsl:number, a table of contents,
     cross-references through a key, and HTML serialization. -->
<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0"
    xmlns:xs="http://www.w3.org/2001/XMLSchema" exclude-result-prefixes="xs">
  <xsl:output method="html" version="5" indent="no"/>
  <xsl:key name="id" match="*[@id]" use="@id"/>

  <xsl:template match="/book">
    <html>
      <head><title><xsl:value-of select="info/title"/></title></head>
      <body>
        <h1><xsl:value-of select="info/title"/></h1>
        <p class="author"><xsl:value-of select="info/author/(firstname, surname)" separator=" "/></p>
        <nav><ul><xsl:apply-templates select="chapter" mode="toc"/></ul></nav>
        <xsl:apply-templates select="chapter"/>
        <xsl:call-template name="index"/>
      </body>
    </html>
  </xsl:template>

  <xsl:template match="chapter | section" mode="toc">
    <li>
      <a href="#{@id}"><xsl:apply-templates select="." mode="number"/>
        <xsl:text> </xsl:text><xsl:value-of select="title"/></a>
      <xsl:if test="section"><ul><xsl:apply-templates select="section" mode="toc"/></ul></xsl:if>
    </li>
  </xsl:template>

  <xsl:template match="chapter" mode="number"><xsl:number format="1."/></xsl:template>
  <xsl:template match="section" mode="number">
    <xsl:number count="chapter | section" level="multiple" format="1.1"/>
  </xsl:template>

  <xsl:template match="chapter">
    <section class="chapter" id="{@id}">
      <h2><xsl:apply-templates select="." mode="number"/><xsl:text> </xsl:text><xsl:value-of select="title"/></h2>
      <xsl:apply-templates select="* except title"/>
    </section>
  </xsl:template>

  <xsl:template match="section">
    <section id="{@id}">
      <xsl:element name="h{min((count(ancestor::section) + 3, 6))}">
        <xsl:apply-templates select="." mode="number"/><xsl:text> </xsl:text><xsl:value-of select="title"/>
      </xsl:element>
      <xsl:apply-templates select="* except title"/>
    </section>
  </xsl:template>

  <xsl:template match="para"><p><xsl:apply-templates/></p></xsl:template>
  <xsl:template match="emphasis"><em><xsl:apply-templates/></em></xsl:template>
  <xsl:template match="code"><code><xsl:apply-templates/></code></xsl:template>
  <xsl:template match="ulink"><a href="{@url}"><xsl:apply-templates/></a></xsl:template>
  <xsl:template match="indexterm"/>
  <xsl:template match="xref">
    <xsl:variable name="target" select="key('id', @linkend)"/>
    <a href="#{@linkend}">
      <xsl:apply-templates select="$target" mode="number"/>
      <xsl:text> </xsl:text>
      <xsl:value-of select="$target/title"/>
    </a>
  </xsl:template>
  <xsl:template match="itemizedlist"><ul><xsl:apply-templates/></ul></xsl:template>
  <xsl:template match="listitem"><li><xsl:apply-templates/></li></xsl:template>
  <xsl:template match="programlisting"><pre><xsl:value-of select="."/></pre></xsl:template>
  <xsl:template match="table">
    <table>
      <caption><xsl:number level="any" format="Table 1: "/><xsl:value-of select="title"/></caption>
      <xsl:for-each select="tgroup/tbody/row">
        <tr class="{if (position() mod 2) then 'odd' else 'even'}">
          <xsl:for-each select="entry"><td><xsl:value-of select="."/></td></xsl:for-each>
        </tr>
      </xsl:for-each>
    </table>
  </xsl:template>

  <xsl:template name="index">
    <section id="index">
      <h2>Index</h2>
      <dl>
        <xsl:for-each-group select="//indexterm" group-by="primary">
          <xsl:sort select="current-grouping-key()"/>
          <dt><xsl:value-of select="current-grouping-key()"/></dt>
          <dd>
            <xsl:for-each select="current-group()">
              <xsl:variable name="s" select="ancestor::section[1]"/>
              <a href="#{$s/@id}"><xsl:value-of select="$s/@id"/></a>
              <xsl:if test="position() ne last()">, </xsl:if>
            </xsl:for-each>
          </dd>
        </xsl:for-each-group>
      </dl>
    </section>
  </xsl:template>
</xsl:stylesheet>
