<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0">
  <!-- One module, so -TC's report doesn't depend on the order of a Java HashMap of module URIs. -->
  <xsl:template match="/">
    <out>
      <xsl:apply-templates select="doc/item"/>
    </out>
  </xsl:template>
  <xsl:template match="item[. = '2']">
    <two/>
  </xsl:template>
  <xsl:template match="item">
    <xsl:value-of select=". * 10"/>
  </xsl:template>
  <xsl:template match="never">
    <xsl:sequence select="'unused'"/>
  </xsl:template>
</xsl:stylesheet>
