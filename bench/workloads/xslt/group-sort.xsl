<?xml version="1.0" encoding="UTF-8"?>
<!-- Grouping, sorting, keys and number formatting over the auction document. -->
<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0">
  <xsl:output method="xml" indent="yes"/>
  <xsl:key name="person" match="person" use="@id"/>
  <xsl:key name="item" match="item" use="@id"/>
  <xsl:template match="/">
    <report>
      <xsl:for-each-group select="site/closed_auctions/closed_auction" group-by="key('item', itemref/@item)/location">
        <xsl:sort select="current-grouping-key()"/>
        <country name="{current-grouping-key()}" sales="{count(current-group())}"
                 total="{format-number(sum(current-group()/price), '#,##0.00')}">
          <xsl:for-each select="current-group()">
            <xsl:sort select="number(price)" order="descending"/>
            <xsl:if test="position() le 5">
              <sale price="{price}" buyer="{key('person', buyer/@person)/name}"
                    item="{key('item', itemref/@item)/name}" date="{date}"/>
            </xsl:if>
          </xsl:for-each>
        </country>
      </xsl:for-each-group>
      <xsl:for-each-group select="site/people/person[profile/age]" group-adjacent="(profile/age idiv 10) * 10">
        <age-run from="{current-grouping-key()}" people="{count(current-group())}"/>
      </xsl:for-each-group>
    </report>
  </xsl:template>
</xsl:stylesheet>
